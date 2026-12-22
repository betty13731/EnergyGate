<?php

class DepsController extends TNA_Controller_Controller
{
    protected $_model_deps;
 
    public function listAction()
    {
        $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
    
        $this->view->page = isset($page) ? $page:1;
 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;

	      $this->view->headTitle('СПП(цеха)');
        $model_deps = $this->_getModelDeps();
       
        $result = $model_deps->fetchEntries($dts);
        $group = 0;
        $grp = array();
        $devices = array();

        foreach ($result as $entry){
	  // Zend_Debug::dump($entry,'ddd');
           if ($group != $entry["group_id"]) {
             // Zend_Debug::dump( $grp[$group],'ddd');

              if ($group != 0) {        
                $grp[$group]["devices"] = $devices;
              }

              $group = $entry["group_id"];
              $grp[$group]["group_id"] = $group;
             
              $grp[$group]["group_name"] = $entry["group_name"];
              $grp[$group]["count"] = $entry["count"];
              $grp[$group]["itog"] = 0; 
              $devices = array();
           } 
           
           $device = $entry["device_id"];
           if ($device!=0){
               $devices[$device]["device"] = $device;
               $devices[$device]["caption"] =  $entry["caption"];
               $devices[$device]["sign"] =  $entry["sign"];
               $devices[$device]["addr"] =  $entry["addr"];
               $devices[$device]["ap"] =  $entry["ap"];
               $devices[$device]["cnt"] =  $entry["cnt"];
               if ($entry["last_time"] != date('Y-m-d 00:00:00',strtotime($dts))) {
                  if ($entry["addr"] !=0)
                     $devices[$device]["error"] =  "Есть данные за ".$entry["last_time"];
                  else
                     $devices[$device]["error"] =  $entry["last_time"];

               } 
               else  $devices[$device]["error"] =  "Полный профиль";
                
               $grp[$group]["itog"] =$grp[$group]["itog"]+$entry["ap"] +$entry["cnt"];                    
           }  
           else   $grp[$group]["itog"] = "-"; 

        }
        if (count($devices) != 0) {
          $grp[$group]["devices"] = $devices;
        }
       // Zend_Debug::dump($grp,'ddd');
	$paginator = Zend_Paginator::factory($grp);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(3000);
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
    }

    protected function _getModelDeps()
    {
        if (null === $this->_model_deps) {
            require_once APPLICATION_PATH . '/models/Deps.php';
            $this->_model_deps = new Model_Deps();
        }
        return $this->_model_deps;
    }
   }

