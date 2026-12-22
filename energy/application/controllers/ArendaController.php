<?php

class ArendaController extends TNA_Controller_Controller
{
    protected $_model_arenda;
    protected $_model_limit;
    public function listAction()
    { 
     $this->getHelper('layout')->setLayout('PrintLayout');
        $this->view->headTitle('Суточное потребление"');
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
	        $dts = date("Y-m-d",strtotime("-1 days",strtotime($dts)));	    
	        }
       else
        {
         $dts = date("Y-m-d",strtotime("+0 months",strtotime($dts)));
         }
        //Zend_Debug::dump($dts,'rrr');
        $this->view->dts = $dts;
        $this->view->page = $page;
        $model = $this->_getModelArenda();
      
        $result = $model->getPower($dts );
        $this->view->caption = 'Журнал диспетчера. Потребление эл. эн-гии';
        foreach ($result as $entry){
            $entry["ap"] = ($entry["ap"]===0) ? "-" :$entry["ap"];
}
        $this->view->items = $result;
//  Zend_Debug::dump($result,'rrr');
    }
   public function journalAction()
    { 
        $this->getHelper('layout')->setLayout('PrintLayout');
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        if ($dts >= date("Y-m-d"))
        {
           $dts = date("Y-m-d");
	         $dts = date("Y-m-d",strtotime("-1 days",strtotime($dts)));
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        
        $model_limit= $this->_getModelLimit();
        $days_in_month = cal_days_in_month(CAL_GREGORIAN,date("m",strtotime($dts)),date("Y",strtotime($dts)));
        
        $result = $model_limit->fetchEntries($dts);
        if (count($result, COUNT_RECURSIVE)==0)
        {              
                 for ($i=1;$i<=$days_in_month;$i++)
                 { 
                   $row = $model_limit->createRow();                
                   $row->datetimestamp = date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$i.' 00:00:00'));
                   $row->save();
                 }               
        }
        $result = $model_limit->fetchEntries($dts);
        $this->view->limit = $result;
      
        $items = array();
        $itogo =0;
        foreach ($result as $row) {
            $id = (int)date('d',strtotime($row['datetimestamp']));
            $items[$id]['id'] = $id;
            $itogo =$itogo+$row['value'];
            $items[$id]['value'] = $row['value'];
            $items[$id]['value_avg'] = $row['value_avg'];
            $items[$id]['koe'] = $row['koe'];
            $items[$id]['itogo'] = $itogo;
        }
        $this->view->items =  $items; 
        $result1 = $model_limit->getDispLaza($dts); 
        $journal = array();
        $current_day = (int)date('d',strtotime($dts));        
        for ($i=1;$i<=$days_in_month;$i++)
        {
            $journal[$i]['id'] = $i;
            $journal[$i]['ap1'] = 0;
            $journal[$i]['ap2'] = 0;
            $journal[$i]['ap3'] = 0;
            $journal[$i]['delta_ap3'] = 0;
            
            $journal[$i]['sum1'] = ($i==1 or $i >$current_day) ? 0 : $journal[$i-1]['sum1'];
            $journal[$i]['sum2'] = ($i==1 or $i >$current_day) ? 0 : $journal[$i-1]['sum2'];
            $journal[$i]['sum3'] = ($i==1 or $i >$current_day) ? 0 : $journal[$i-1]['sum3'];
            $journal[$i]['delta_sum3'] = ($i==1 or $i >$current_day) ? 0 : $journal[$i-1]['delta_sum3'];
            foreach ($result1 as $row) {
                if ($row['id']==$i)
                {
                  $journal[$i]['ap1'] += $row['ap1'];
                  $journal[$i]['ap2'] += $row['ap2'];
                  $journal[$i]['ap3'] += $row['ap3'];
                  $journal[$i]['delta_ap3'] += $row['ap3'] - $items[$i]['value'];
                  $journal[$i]['sum1']+= $row['ap1'];
                  $journal[$i]['sum2']+= $row['ap2'];
                  $journal[$i]['sum3']+= $row['ap3'];
                  $journal[$i]['delta_sum3'] += $row['ap3'] - $items[$i]['value'];
                }
            }
        }
        $this->view->journal =  $journal; 
      //  Zend_Debug::dump($journal,'journal');
    }  
   protected function _getModelArenda()
    {
        if (null === $this->_model_arenda) {
            require_once APPLICATION_PATH . '/models/Arenda.php';
            $this->_model_arenda = new Model_Arenda();
        }
        return $this->_model_arenda;
    }
       protected function _getModelLimit()
    {
        if (null === $this->_model_limit) {
            require_once APPLICATION_PATH . '/models/Limit.php';
            $this->_model_limit = new Model_Limit();
        }
        return $this->_model_limit;
    }
}