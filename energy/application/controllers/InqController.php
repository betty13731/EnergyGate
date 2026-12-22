<?php

class InqController extends TNA_Controller_Controller
{
    protected $_model;

    //public function init()
    //{
        /* Initialize action controller here */
    //}

    public function listAction()
    {
	$this->view->headTitle('Список опросов приборов');
        $act = 'index';
	$rurl = $this->_getParam('rurl');
        if (!isset($rurl)) {
            $rurl = 'device';
            $act  = 'list';
        }
        $model = $this->_getModel();
        $result = $model->fetchEntries();


	$paginator = Zend_Paginator::factory($result);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(80);

        $items = array();
        foreach ($paginator as $entry){
          $items[] = '<a href="'.$this->view->url(array('controller'=>$rurl,'action'=>$act,'dts'=>$this->view->escape($entry['inquiry_datetimestamp'])), 'default', true).'">'.$entry['inquiry_datetimestamp'].'</a>'; 
        }

        $this->view->items = $items;
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
    }

    protected function _getModel()
    {
        if (null === $this->_model) {
            require_once APPLICATION_PATH . '/models/ListInq.php';
            $this->_model = new Model_ListInq();
        }
        return $this->_model;
    }


}

